using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.Vfx;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class VoidPathSkillsChoreographyAndUxTests
    {
        private static readonly string[] AllVoidSkillIds =
        {
            ClonePathCatalog.VazToqueEntropia,
            ClonePathCatalog.VazNevoaVenenosa,
            ClonePathCatalog.VazInvocarEspectro,
            ClonePathCatalog.VazMaldicaoAbissal,
            ClonePathCatalog.VazChuvaMeteoros,
            ClonePathCatalog.VazBuracoNegro,
            ClonePathCatalog.VazColapsoApocalipse
        };

        private static string ResolveGameAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(candidate)) return candidate;
                string direct = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(direct, "Scripts"))) return direct;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets");
        }

        private static bool IsForbiddenIconCodePoint(int cp)
        {
            if (cp >= 0x1F000) return true;
            if (cp == 0xFE0F) return true;
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            if (cp >= 0x2600 && cp <= 0x26FF && cp != 0x2605) return true;
            if (cp >= 0x2700 && cp <= 0x27BF && cp != 0x2713 && cp != 0x2715 && cp != 0x2726) return true;
            if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
            if (cp == 0x21BA || cp == 0x21BB || cp == 0x21C4 || cp == 0x21C5
                || cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8)
                return true;
            return false;
        }

        private static int ReadBigEndianInt32(byte[] buffer, int offset)
        {
            return (buffer[offset] << 24)
                 | (buffer[offset + 1] << 16)
                 | (buffer[offset + 2] << 8)
                 | buffer[offset + 3];
        }

        private static string ExtractMethodBody(string source, string methodSignatureToken)
        {
            int sigIdx = source.IndexOf(methodSignatureToken, StringComparison.Ordinal);
            Assert.GreaterOrEqual(sigIdx, 0, $"Assinatura de método não encontrada: {methodSignatureToken}");
            int openIdx = source.IndexOf('{', sigIdx);
            Assert.Greater(openIdx, sigIdx, $"Chave de abertura não encontrada para: {methodSignatureToken}");

            int depth = 0;
            for (int i = openIdx; i < source.Length; i++)
            {
                if (source[i] == '{') depth++;
                else if (source[i] == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(openIdx, i - openIdx + 1);
                }
            }
            Assert.Fail($"Chave de fechamento não encontrada para: {methodSignatureToken}");
            return string.Empty;
        }

        private static string ExtractSwitchCaseBlock(string source, string caseToken)
        {
            int caseIdx = source.IndexOf(caseToken, StringComparison.Ordinal);
            Assert.GreaterOrEqual(caseIdx, 0, $"Case não encontrado: {caseToken}");
            int openIdx = source.IndexOf('{', caseIdx);
            Assert.Greater(openIdx, caseIdx, $"Bloco de chaves não encontrado para: {caseToken}");

            int depth = 0;
            for (int i = openIdx; i < source.Length; i++)
            {
                if (source[i] == '{') depth++;
                else if (source[i] == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(openIdx, i - openIdx + 1);
                }
            }
            Assert.Fail($"Chave de fechamento não encontrada para case: {caseToken}");
            return string.Empty;
        }

        [Test]
        public void VoidPathController_ResolvesAll7Skills_AndRejectsUnrelatedIds()
        {
            Assert.AreEqual(VoidPathSkillsChoreographyController.VoidPathSkillKind.EntropyTouch,
                VoidPathSkillsChoreographyController.ResolveKind(ClonePathCatalog.VazToqueEntropia));
            Assert.AreEqual(VoidPathSkillsChoreographyController.VoidPathSkillKind.PlagueMist,
                VoidPathSkillsChoreographyController.ResolveKind(ClonePathCatalog.VazNevoaVenenosa));
            Assert.AreEqual(VoidPathSkillsChoreographyController.VoidPathSkillKind.SummonSpecter,
                VoidPathSkillsChoreographyController.ResolveKind(ClonePathCatalog.VazInvocarEspectro));
            Assert.AreEqual(VoidPathSkillsChoreographyController.VoidPathSkillKind.AbyssalCurse,
                VoidPathSkillsChoreographyController.ResolveKind(ClonePathCatalog.VazMaldicaoAbissal));
            Assert.AreEqual(VoidPathSkillsChoreographyController.VoidPathSkillKind.DarkMeteorRain,
                VoidPathSkillsChoreographyController.ResolveKind(ClonePathCatalog.VazChuvaMeteoros));
            Assert.AreEqual(VoidPathSkillsChoreographyController.VoidPathSkillKind.BlackHoleSingularity,
                VoidPathSkillsChoreographyController.ResolveKind(ClonePathCatalog.VazBuracoNegro));
            Assert.AreEqual(VoidPathSkillsChoreographyController.VoidPathSkillKind.SupremeEclipse,
                VoidPathSkillsChoreographyController.ResolveKind(ClonePathCatalog.VazColapsoApocalipse));

            foreach (string id in AllVoidSkillIds)
            {
                Assert.IsTrue(VoidPathSkillsChoreographyController.IsVoidPathChoreographySkill(id),
                    $"IsVoidPathChoreographySkill deveria aceitar {id}.");
            }

            string[] rejected = { null, "", "   ", "unknown_skill", ClonePathCatalog.SolChamaAurora, ClonePathCatalog.EteLaminaCronos };
            foreach (string bad in rejected)
            {
                Assert.AreEqual(VoidPathSkillsChoreographyController.VoidPathSkillKind.None,
                    VoidPathSkillsChoreographyController.ResolveKind(bad),
                    $"ResolveKind deveria retornar None para '{bad ?? "<null>"}'.");
                Assert.IsFalse(VoidPathSkillsChoreographyController.IsVoidPathChoreographySkill(bad),
                    $"IsVoidPathChoreographySkill deveria rejeitar '{bad ?? "<null>"}'.");
            }
        }

        [Test]
        public void VoidPathAssets_All76SpritesExist_Are512x512RgbaTransparent_WithMetas()
        {
            string[] names = VoidPathSkillsChoreographyController.AllRequiredSpriteNames;
            Assert.IsNotNull(names);
            Assert.AreEqual(76, names.Length, "AllRequiredSpriteNames deve listar exatamente 76 sprites.");

            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenGuids = new HashSet<string>(StringComparer.Ordinal);
            var guidRegex = new Regex(@"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline);
            byte[] pngSig = { 137, 80, 78, 71, 13, 10, 26, 10 };

            string assetsRoot = ResolveGameAssetsRoot();
            string vfxDir = Path.Combine(assetsRoot, "Resources", "VFX", "VoidPathSkills");
            Assert.IsTrue(Directory.Exists(vfxDir), $"Pasta de sprites ausente: {vfxDir}");
            Assert.IsTrue(File.Exists(vfxDir + ".meta"), $"Meta da pasta ausente: {vfxDir}.meta");

            foreach (string spriteName in names)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(spriteName), "Nome de sprite vazio em AllRequiredSpriteNames.");
                Assert.IsTrue(seenNames.Add(spriteName), $"Nome de sprite duplicado em AllRequiredSpriteNames: {spriteName}");

                string pngPath = Path.Combine(vfxDir, spriteName + ".png");
                string metaPath = pngPath + ".meta";

                Assert.IsTrue(File.Exists(pngPath), $"Sprite PNG ausente: {spriteName}.png");
                Assert.IsTrue(File.Exists(metaPath), $"Meta ausente: {spriteName}.png.meta");

                var fi = new FileInfo(pngPath);
                Assert.Greater(fi.Length, 5 * 1024, $"Sprite {spriteName}.png suspeitamente pequeno ({fi.Length} bytes).");

                byte[] header = new byte[26];
                using (var fs = File.OpenRead(pngPath))
                {
                    int read = fs.Read(header, 0, header.Length);
                    Assert.AreEqual(header.Length, read, $"Cabeçalho PNG truncado em {spriteName}.png");
                }

                for (int i = 0; i < 8; i++)
                    Assert.AreEqual(pngSig[i], header[i], $"Assinatura PNG inválida em {spriteName}.png");

                Assert.AreEqual((byte)'I', header[12], $"Chunk IHDR inválido em {spriteName}.png");
                Assert.AreEqual((byte)'H', header[13], $"Chunk IHDR inválido em {spriteName}.png");
                Assert.AreEqual((byte)'D', header[14], $"Chunk IHDR inválido em {spriteName}.png");
                Assert.AreEqual((byte)'R', header[15], $"Chunk IHDR inválido em {spriteName}.png");

                int width = ReadBigEndianInt32(header, 16);
                int height = ReadBigEndianInt32(header, 20);
                byte bitDepth = header[24];
                byte colorType = header[25];

                Assert.AreEqual(512, width, $"Largura inválida em {spriteName}.png (esperado 512).");
                Assert.AreEqual(512, height, $"Altura inválida em {spriteName}.png (esperado 512).");
                Assert.AreEqual(8, bitDepth, $"Bit depth inválido em {spriteName}.png (esperado 8).");
                Assert.AreEqual(6, colorType, $"Color type inválido em {spriteName}.png (esperado 6 = RGBA).");

                string metaContent = File.ReadAllText(metaPath);
                Match guidMatch = guidRegex.Match(metaContent);
                Assert.IsTrue(guidMatch.Success, $"GUID 32-hex minúsculo ausente ou inválido em {spriteName}.png.meta");
                Assert.IsTrue(seenGuids.Add(guidMatch.Groups[1].Value),
                    $"GUID duplicado entre sprites do Vazio: {spriteName}.png.meta ({guidMatch.Groups[1].Value})");
            }
        }

        [Test]
        public void VoidPathHud_MapsAll7Skills_AndExposesScreenSpaceEclipseAndSpecterApis()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");

            foreach (string id in AllVoidSkillIds)
            {
                string res = CompactSceneVitalsAndClassBarHud.ResolveVoidHudFrameResource(id);
                Assert.IsFalse(string.IsNullOrEmpty(res), $"ResolveVoidHudFrameResource retornou vazio para {id}.");
                StringAssert.StartsWith("VFX/VoidPathSkills/", res, $"Recurso HUD fora da pasta VoidPathSkills para {id}.");
                string fullPng = Path.Combine(resourcesRoot, res.Replace('/', Path.DirectorySeparatorChar) + ".png");
                Assert.IsTrue(File.Exists(fullPng), $"PNG de moldura HUD não encontrado em disco para {id}: {fullPng}");
            }

            Assert.IsNull(CompactSceneVitalsAndClassBarHud.ResolveVoidHudFrameResource(null));
            Assert.IsNull(CompactSceneVitalsAndClassBarHud.ResolveVoidHudFrameResource(""));
            Assert.IsNull(CompactSceneVitalsAndClassBarHud.ResolveVoidHudFrameResource(ClonePathCatalog.SolChamaAurora));

            string hudPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "CompactSceneVitalsAndClassBarHud.cs");
            string hudSrc = File.ReadAllText(hudPath);

            StringAssert.Contains("public static void TriggerVoidPathSlotFeedback(", hudSrc);
            StringAssert.Contains("public static void TriggerVoidEclipseHudSequence(", hudSrc);
            StringAssert.Contains("public static void NotifyVoidEclipseMeteor(", hudSrc);
            StringAssert.Contains("public static void TriggerVoidEclipseClosingSweep(", hudSrc);
            StringAssert.Contains("public static void NotifyVoidSpecterActive(", hudSrc);
            StringAssert.Contains("VoidEclipseScreenSpaceHud", hudSrc);

            int voidSectionStart = hudSrc.IndexOf("public static string ResolveVoidHudFrameResource(", StringComparison.Ordinal);
            Assert.Greater(voidSectionStart, 0);
            int voidSectionEnd = hudSrc.IndexOf("private static void ApplyReadyFlash(", voidSectionStart, StringComparison.Ordinal);
            Assert.Greater(voidSectionEnd, voidSectionStart);
            string voidSection = hudSrc.Substring(voidSectionStart, voidSectionEnd - voidSectionStart);

            for (int i = 0; i < voidSection.Length; i++)
            {
                int cp = char.IsHighSurrogate(voidSection, i) && i + 1 < voidSection.Length && char.IsLowSurrogate(voidSection, i + 1)
                    ? char.ConvertToUtf32(voidSection, i++)
                    : voidSection[i];
                Assert.IsFalse(IsForbiddenIconCodePoint(cp),
                    $"Glifo/emoji Unicode proibido U+{cp:X4} encontrado na seção do Vazio em CompactSceneVitalsAndClassBarHud.cs.");
            }
        }

        [Test]
        public void VoidPathEffects_ZeroCreatePrimitive_AndFullRuntimeWiring()
        {
            string assetsRoot = ResolveGameAssetsRoot();

            string effectsPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "ClonePathWorldEffectsController.cs");
            string effectsSrc = File.ReadAllText(effectsPath);

            string[] voidEffectMethods =
            {
                "public static VoidSpecterVisualHandle SpawnVoidSpecterVisual(",
                "public static GameObject SpawnBlackHoleSingularityVisual(",
                "public static GameObject SpawnDarkMeteorDropVisual("
            };

            foreach (string sig in voidEffectMethods)
            {
                string body = ExtractMethodBody(effectsSrc, sig);
                StringAssert.DoesNotContain("CreatePrimitive(", body, $"{sig} não pode usar CreatePrimitive.");
                StringAssert.DoesNotContain("CreateNoColliderPrimitive(", body, $"{sig} não pode usar CreateNoColliderPrimitive.");
                StringAssert.DoesNotContain("CreateOrbitRing(", body, $"{sig} não pode usar CreateOrbitRing.");
                StringAssert.Contains("CreateVoidQuadLayer(", body, $"{sig} deve usar CreateVoidQuadLayer com sprites AAA do Vazio.");
            }

            string directorPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "Vfx", "SkillMultiStageChoreographyDirector.cs");
            string directorSrc = File.ReadAllText(directorPath);
            StringAssert.Contains("VoidPathSkillsChoreographyController.IsVoidPathChoreographySkill(", directorSrc);
            StringAssert.Contains("VoidPathSkillsChoreographyController.Trigger(", directorSrc);

            string aetherPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "AetherMagicArtEffect3DController.cs");
            string aetherSrc = File.ReadAllText(aetherPath);
            StringAssert.Contains("VoidPathSkillsChoreographyController.IsVoidPathChoreographySkill(", aetherSrc);
            StringAssert.Contains("VoidPathSkillsChoreographyController.Trigger(", aetherSrc);

            string combatPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "KharDunWorldCombatController.ClonePathLogic.cs");
            string combatSrc = File.ReadAllText(combatPath);
            StringAssert.Contains("VoidPathSkillsChoreographyController.Trigger(", combatSrc);
            StringAssert.Contains("VoidPathSkillsChoreographyController.TriggerPlagueMist(", combatSrc);
            StringAssert.Contains("VoidPathSkillsChoreographyController.TriggerAbyssalCurse(", combatSrc);
            StringAssert.Contains("VoidPathSkillsChoreographyController.TriggerDarkMeteorRain(", combatSrc);
            StringAssert.Contains("VoidPathSkillsChoreographyController.TriggerSupremeEclipse(", combatSrc);
            StringAssert.Contains("VoidPathSkillsChoreographyController.PlaySpecterStrike(", combatSrc);
            StringAssert.Contains("VoidPathSkillsChoreographyController.PlaySpecterDismiss(", combatSrc);
            StringAssert.Contains("VoidPathSkillsChoreographyController.PlayPlagueMistTickPulse(", combatSrc);
            StringAssert.Contains("CompactSceneVitalsAndClassBarHud.NotifyVoidEclipseMeteor(", combatSrc);
            StringAssert.Contains("CompactSceneVitalsAndClassBarHud.NotifyVoidSpecterActive(", combatSrc);

            string[] voidCases =
            {
                "case ClonePathCatalog.VazInvocarEspectro:",
                "case ClonePathCatalog.VazToqueEntropia:",
                "case ClonePathCatalog.VazNevoaVenenosa:",
                "case ClonePathCatalog.VazMaldicaoAbissal:",
                "case ClonePathCatalog.VazChuvaMeteoros:",
                "case ClonePathCatalog.VazBuracoNegro:",
                "case ClonePathCatalog.VazColapsoApocalipse:"
            };
            foreach (string c in voidCases)
            {
                string caseBody = ExtractSwitchCaseBlock(combatSrc, c);
                StringAssert.DoesNotContain("\u2726", caseBody,
                    $"Glifo '✦' deve permanecer removido dos toasts/feedbacks de {c}.");
            }
        }

        [Test]
        public void VoidPathProfiles_Have7DistinctUiUxStyles_AndValidMasterArtKeys()
        {
            var masterKeys = new HashSet<string>(SkillCinematicsAndUxCatalog.MasterArtKeys, StringComparer.Ordinal);
            var styles = new HashSet<SkillUiUxStyle>();

            foreach (string id in AllVoidSkillIds)
            {
                Assert.IsTrue(SkillCinematicsAndUxCatalog.HasExplicitProfile(id),
                    $"Perfil explícito ausente em SkillCinematicsAndUxCatalog para {id}.");

                SkillMasterUxProfile profile = SkillCinematicsAndUxCatalog.GetProfile(id);
                Assert.IsNotNull(profile, $"GetProfile retornou null para {id}.");
                Assert.AreEqual(id, profile.SkillId, $"SkillId divergente no perfil de {id}.");
                Assert.AreEqual(7, profile.StageCount, $"Perfil do Vazio {id} deve ter 7 estágios.");
                Assert.IsTrue(styles.Add(profile.UiUxStyle),
                    $"SkillUiUxStyle duplicado entre as skills do Vazio: {profile.UiUxStyle} ({id}).");

                Assert.IsNotNull(profile.Ground, $"Ground cue nulo para {id}.");
                Assert.IsTrue(masterKeys.Contains(profile.Ground.GroundArtKey),
                    $"GroundArtKey inválido '{profile.Ground.GroundArtKey}' em {id} (não está em MasterArtKeys).");

                foreach (SkillStageCue stage in profile.Stages)
                {
                    Assert.IsNotNull(stage, $"Stage cue nulo em {id}.");
                    Assert.IsTrue(masterKeys.Contains(stage.StageArtKey),
                        $"StageArtKey inválido '{stage.StageArtKey}' no estágio {stage.StageIndex} de {id} (não está em MasterArtKeys).");
                }
            }

            Assert.AreEqual(7, styles.Count, "As 7 habilidades do Caminho do Vazio devem possuir 7 SkillUiUxStyle distintos.");
        }
    }
}
